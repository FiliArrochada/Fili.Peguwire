using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Workspaces;

/// <summary>
/// Core document <c>peguwire.board</c> (design 38, D112–D114, C16): each agent's own task line, the lead's lanes with
/// their holders and queues, the lead's schedule of checks, and grants as the lead wrote them, for the person's eyes
/// only. Every word in it is an agent's: shown as written, never logged, never the person's approval. Name and fields
/// frozen once published. Every edit is pure, so a write that clashes is read and applied again.
/// </summary>
public sealed record BoardDocument
{
    /// <summary>The core document's name.</summary>
    public const string Name = "peguwire.board";

    /// <summary>The role whose terminal writes the lanes, queues, schedule and grants (design 38 §3).</summary>
    public const string LeadRole = "lead";

    /// <summary>The version this build reads and writes. A higher one is shown but never written.</summary>
    public const int SupportedVersion = 1;

    /// <summary>The longest text kept, in characters: a line, not a report.</summary>
    public const int MaxText = 200;

    /// <summary>The longest lane name or holder, in characters.</summary>
    public const int MaxName = 32;

    /// <summary>The most lanes, items in one queue, checks and grants (the core takes at most 1 MiB a document).</summary>
    public const int MaxLanes = 32, MaxQueue = 50, MaxChecks = 20, MaxGrants = 20;

    /// <summary>The furthest end a grant may have.</summary>
    public static readonly TimeSpan LongestGrant = TimeSpan.FromDays(14);

    /// <summary>How long a grant past its end is still kept (shown dimmed) before a write drops it.</summary>
    public static readonly TimeSpan EndedGrantKept = TimeSpan.FromDays(1);

    /// <summary>An empty document, as when the core has never stored one.</summary>
    public static readonly BoardDocument Empty = new();

    /// <summary>Version.</summary>
    [JsonPropertyName("v")]
    public int V { get; init; } = SupportedVersion;

    /// <summary>Each terminal's own task line, by address; written only by that terminal (D113).</summary>
    [JsonPropertyName("tasks")]
    public IReadOnlyDictionary<string, BoardTask> Tasks { get; init; } = new Dictionary<string, BoardTask>();

    /// <summary>The lead's lanes, in the order it made them.</summary>
    [JsonPropertyName("lanes")]
    public IReadOnlyList<BoardLane> Lanes { get; init; } = [];

    /// <summary>The lead's next checks, in the order it added them.</summary>
    [JsonPropertyName("schedule")]
    public IReadOnlyList<BoardCheck> Schedule { get; init; } = [];

    /// <summary>Grants as the lead wrote them: shown only by the app, counted only by the command (design 38 §2.1).</summary>
    [JsonPropertyName("grants")]
    public IReadOnlyList<BoardGrant> Grants { get; init; } = [];

    /// <summary>The terminal that last wrote the lead's part.</summary>
    [JsonPropertyName("by")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? By { get; init; }

    /// <summary>When the lead's part was last written, Unix milliseconds; 0 when never.</summary>
    [JsonPropertyName("at")]
    public long At { get; init; }

    /// <summary>Fields a newer build wrote, kept on every write.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>True when this build may write it (never one a newer build wrote).</summary>
    [JsonIgnore]
    public bool Writable => V <= SupportedVersion;

    // ── tasks (any terminal, its own line) ─────────────────────────────────────────────────────────────────────────

    /// <summary>This document with <paramref name="address"/>'s task line set to <paramref name="text"/> (one line, cut), or taken away when it is blank.</summary>
    public BoardDocument WithTask(string address, string text, long now)
    {
        var tasks = new Dictionary<string, BoardTask>(Tasks);
        var line = OneLine(text);
        if (line.Length == 0)
            tasks.Remove(address);
        else
            tasks[address] = new BoardTask { Text = line, At = now, Extra = Tasks.GetValueOrDefault(address)?.Extra };
        return this with { Tasks = tasks };
    }

    /// <summary>
    /// This document without the task lines of terminals not in <paramref name="live"/> and without grants ended more
    /// than <see cref="EndedGrantKept"/> before <paramref name="now"/>. Every write prunes, so an ended terminal's
    /// line goes with the next write.
    /// </summary>
    public BoardDocument Pruned(IReadOnlySet<string> live, long now) => this with
    {
        Tasks = Tasks.Where(t => live.Contains(t.Key)).ToDictionary(t => t.Key, t => t.Value),
        Grants = Grants.Where(g => now - g.Until <= (long)EndedGrantKept.TotalMilliseconds).ToList(),
    };

    // ── the lead's part ────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Makes lane <paramref name="name"/>, or changes its holder when <paramref name="holder"/> is given (empty: no one).</summary>
    public BoardChange Lane(string name, string? holder)
    {
        if (!IsName(name))
            return BoardChange.No($"a lane's name is one line of 1 to {MaxName} characters");
        if (holder is { Length: > 0 } && !IsName(holder))
            return BoardChange.No($"a holder is a role or a terminal, 1 to {MaxName} characters");
        var at = IndexOf(name);
        if (at < 0 && Lanes.Count >= MaxLanes)
            return BoardChange.No($"the board holds at most {MaxLanes} lanes; remove one first");
        var lanes = Lanes.ToList();
        var lane = at < 0 ? new BoardLane { Name = name.Trim() } : lanes[at];
        if (holder is not null)
            lane = lane with { Holder = holder.Trim().Length == 0 ? null : holder.Trim() };
        if (at < 0) lanes.Add(lane);
        else lanes[at] = lane;
        return BoardChange.To(this with { Lanes = lanes });
    }

    /// <summary>Takes lane <paramref name="name"/> away, its queue with it.</summary>
    public BoardChange WithoutLane(string name) =>
        IndexOf(name) < 0 ? NoLane(name) : BoardChange.To(this with { Lanes = Lanes.Where(l => l.Name != name.Trim()).ToList() });

    /// <summary>Adds an item to the end of <paramref name="lane"/>'s queue, meant for <paramref name="forWhom"/> when given.</summary>
    public BoardChange Queue(string lane, string text, string? forWhom)
    {
        var at = IndexOf(lane);
        if (at < 0)
            return NoLane(lane);
        if (OneLine(text).Length == 0)
            return BoardChange.No("say what the item is");
        if (forWhom is not null && !IsName(forWhom))
            return BoardChange.No($"--for is a role or a terminal, 1 to {MaxName} characters");
        if (Lanes[at].Queue.Count >= MaxQueue)
            return BoardChange.No($"a queue holds at most {MaxQueue} items; mark some done first");
        return EditLane(at, l => l with { Queue = l.Queue.Append(new BoardItem { Text = OneLine(text), For = forWhom?.Trim() }).ToList() });
    }

    /// <summary>
    /// Marks item <paramref name="number"/> (from 1) of <paramref name="lane"/>'s queue given to <paramref name="to"/> at
    /// <paramref name="now"/> (C16). It stays on the board until it is done, so a restarted lead sees what is out and with whom.
    /// </summary>
    public BoardChange Give(string lane, int number, string to, long now)
    {
        var at = IndexOf(lane);
        if (at < 0)
            return NoLane(lane);
        if (!IsName(to))
            return BoardChange.No($"--to is a role or a terminal, 1 to {MaxName} characters");
        if (number < 1 || number > Lanes[at].Queue.Count)
            return NoItem(lane, number);
        return EditLane(at, l =>
        {
            var queue = l.Queue.ToList();
            queue[number - 1] = queue[number - 1] with { GivenTo = to.Trim(), GivenAt = now };
            return l with { Queue = queue };
        });
    }

    /// <summary>Takes item <paramref name="number"/> (from 1) out of <paramref name="lane"/>'s queue: it is done.</summary>
    public BoardChange Done(string lane, int number)
    {
        var at = IndexOf(lane);
        if (at < 0)
            return NoLane(lane);
        if (number < 1 || number > Lanes[at].Queue.Count)
            return NoItem(lane, number);
        return EditLane(at, l => l with { Queue = l.Queue.Where((_, i) => i != number - 1).ToList() });
    }

    /// <summary>Adds a check falling due at <paramref name="due"/> (Unix milliseconds).</summary>
    public BoardChange Check(string text, long due)
    {
        if (OneLine(text).Length == 0)
            return BoardChange.No("say what the check is");
        if (Schedule.Count >= MaxChecks)
            return BoardChange.No($"the schedule holds at most {MaxChecks} checks; mark some done first");
        return BoardChange.To(this with { Schedule = Schedule.Append(new BoardCheck { Text = OneLine(text), Due = due }).ToList() });
    }

    /// <summary>Takes check <paramref name="number"/> (from 1, in the order added) off the schedule.</summary>
    public BoardChange CheckDone(int number) =>
        number < 1 || number > Schedule.Count
            ? BoardChange.No($"the schedule has no check {number}; see peguwire board")
            : BoardChange.To(this with { Schedule = Schedule.Where((_, i) => i != number - 1).ToList() });

    /// <summary>
    /// Adds a grant: the person's words as the lead heard them, for <paramref name="to"/>, until <paramref name="until"/>,
    /// which must be after <paramref name="now"/> and at most <see cref="LongestGrant"/> after it. Display for the person
    /// only (design 38 §2.1): no agent reads it back as approval.
    /// </summary>
    public BoardChange Grant(string to, string words, long until, long now)
    {
        if (!IsName(to))
            return BoardChange.No($"a grant is for a role or a terminal, 1 to {MaxName} characters");
        if (OneLine(words).Length == 0)
            return BoardChange.No("give the person's words");
        if (until <= now || until - now > (long)LongestGrant.TotalMilliseconds)
            return BoardChange.No($"--until is after now and at most {LongestGrant.TotalDays:0} days ahead");
        if (Grants.Count >= MaxGrants)
            return BoardChange.No($"the board holds at most {MaxGrants} grants; remove one first");
        return BoardChange.To(this with { Grants = Grants.Append(new BoardGrant { To = to.Trim(), Words = OneLine(words), Until = until, At = now }).ToList() });
    }

    /// <summary>Takes grant <paramref name="number"/> (from 1, in the order added) away.</summary>
    public BoardChange WithoutGrant(int number) =>
        number < 1 || number > Grants.Count
            ? BoardChange.No($"the board has no grant {number}")
            : BoardChange.To(this with { Grants = Grants.Where((_, i) => i != number - 1).ToList() });

    /// <summary>This document stamped as written by the lead's <paramref name="by"/> at <paramref name="now"/>.</summary>
    public BoardDocument WrittenBy(string? by, long now) => this with { By = by, At = now };

    // ── reading ────────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>How many checks are due at <paramref name="now"/>.</summary>
    public int Due(long now) => Schedule.Count(c => c.Due <= now);

    /// <summary>When the next check not yet due falls due, or null when none is waiting.</summary>
    public long? NextDue(long now) => Schedule.Where(c => c.Due > now).Select(c => (long?)c.Due).Min();

    int IndexOf(string lane)
    {
        var name = lane.Trim();
        for (var i = 0; i < Lanes.Count; i++)
            if (Lanes[i].Name == name)
                return i;
        return -1;
    }

    BoardChange EditLane(int at, Func<BoardLane, BoardLane> edit)
    {
        var lanes = Lanes.ToList();
        lanes[at] = edit(lanes[at]);
        return BoardChange.To(this with { Lanes = lanes });
    }

    static BoardChange NoLane(string lane) => BoardChange.No($"the board has no lane {lane}; see peguwire board");

    static BoardChange NoItem(string lane, int number) => BoardChange.No($"lane {lane} has no item {number}; see peguwire board");

    static bool IsName(string text) => text.Trim() is { Length: > 0 and <= MaxName } t && !t.Any(char.IsControl);

    /// <summary><paramref name="text"/> on one line (line breaks and other control characters as spaces), trimmed, cut to <see cref="MaxText"/>.</summary>
    public static string OneLine(string? text)
    {
        var line = new string((text ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        return line.Length > MaxText ? line[..MaxText] : line;
    }

    /// <summary>The stored value read leniently: never written yet is empty; unreadable is never overwritten.</summary>
    public static BoardDocument Parse(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            return Empty;
        try
        {
            var read = value.Deserialize(BoardJsonContext.Default.BoardDocument) ?? Empty;
            // The generator writes null over a default the JSON omits: what lacks its words is dropped.
            return read with
            {
                Tasks = (read.Tasks ?? new Dictionary<string, BoardTask>()).Where(t => t.Value is { Text.Length: > 0 }).ToDictionary(t => t.Key, t => t.Value),
                Lanes = (read.Lanes ?? []).Where(l => l is { Name.Length: > 0 })
                    .Select(l => l with { Queue = (l.Queue ?? []).Where(i => i is { Text.Length: > 0 }).ToList() }).ToList(),
                Schedule = (read.Schedule ?? []).Where(c => c is { Text.Length: > 0 }).ToList(),
                Grants = (read.Grants ?? []).Where(g => g is { To.Length: > 0, Words.Length: > 0 }).ToList(),
            };
        }
        catch (JsonException)
        {
            return Empty with { V = int.MaxValue };
        }
    }

    /// <summary>The value to store.</summary>
    public JsonElement ToJson() => JsonSerializer.SerializeToElement(this, BoardJsonContext.Default.BoardDocument);
}

/// <summary>An edit's outcome: the next document, or why it was refused (said to the agent as written).</summary>
public sealed record BoardChange(BoardDocument? Next, string? Refused)
{
    public static BoardChange To(BoardDocument next) => new(next, null);
    public static BoardChange No(string why) => new(null, why);
}

/// <summary>A terminal's own line: what it is doing, in its words.</summary>
public sealed record BoardTask
{
    [JsonPropertyName("text")]
    public string Text { get; init; } = "";

    /// <summary>When it was written, Unix milliseconds.</summary>
    [JsonPropertyName("at")]
    public long At { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>A lane of work: its name, who holds it (a role or an address, resolved when read), and its queue.</summary>
public sealed record BoardLane
{
    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    [JsonPropertyName("holder")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Holder { get; init; }

    [JsonPropertyName("queue")]
    public IReadOnlyList<BoardItem> Queue { get; init; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>An item of a queue: queued (maybe meant for someone), or given to someone and when, until it is done (C16).</summary>
public sealed record BoardItem
{
    [JsonPropertyName("text")]
    public string Text { get; init; } = "";

    /// <summary>Who it is meant for once given, when the lead said.</summary>
    [JsonPropertyName("for")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? For { get; init; }

    /// <summary>Who it was given to; null while it is still queued.</summary>
    [JsonPropertyName("given_to")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GivenTo { get; init; }

    /// <summary>When it was given, Unix milliseconds; 0 while queued.</summary>
    [JsonPropertyName("given_at")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long GivenAt { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>A check the lead means to make, and when it falls due.</summary>
public sealed record BoardCheck
{
    [JsonPropertyName("text")]
    public string Text { get; init; } = "";

    /// <summary>When it falls due, Unix milliseconds.</summary>
    [JsonPropertyName("due")]
    public long Due { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>A grant as the lead wrote it: for whom, the person's words as heard, until when. Never anyone's approval.</summary>
public sealed record BoardGrant
{
    [JsonPropertyName("to")]
    public string To { get; init; } = "";

    [JsonPropertyName("words")]
    public string Words { get; init; } = "";

    /// <summary>When it ends, Unix milliseconds.</summary>
    [JsonPropertyName("until")]
    public long Until { get; init; }

    /// <summary>When the lead wrote it, Unix milliseconds.</summary>
    [JsonPropertyName("at")]
    public long At { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

[JsonSerializable(typeof(BoardDocument))]
internal sealed partial class BoardJsonContext : JsonSerializerContext;
