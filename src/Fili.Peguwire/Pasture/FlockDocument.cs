using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using HerdrNet.Model;

namespace Fili.Peguwire.Pasture;

/// <summary>
/// Core document <c>peguwire.flock</c> (design 23 §D/§P, ADR-0024): what each sheep <i>is</i>, by id. A
/// sheep is a logical agent: its id rides on its terminal as label <c>peguwire.sheep</c>, which
/// <i>Start again</i> carries to the new terminal, so the sheep outlives any one terminal. Both names are
/// frozen once published. Every level keeps fields it does not know in <c>Extra</c>; edits return a new
/// document, or the same instance when nothing changed (so no write follows).
/// </summary>
public sealed record FlockDocument
{
    /// <summary>The core document's name.</summary>
    public const string Name = "peguwire.flock";

    /// <summary>The terminal label carrying a terminal's sheep id: <c>peguwire.sheep=&lt;id&gt;</c>.</summary>
    public const string SheepLabel = "peguwire.sheep";

    /// <summary>The version this build reads and writes. A higher one is shown but never written.</summary>
    public const int SupportedVersion = 1;

    /// <summary>Retired sheep kept (their looks recoverable); the longest retired go first.</summary>
    public const int RetiredKept = 100;

    /// <summary>Earlier terminals kept per sheep.</summary>
    public const int PastKept = 20;

    public static readonly FlockDocument Empty = new();

    [JsonPropertyName("v")]
    public int V { get; init; } = SupportedVersion;

    /// <summary>Every sheep, by id.</summary>
    public IReadOnlyDictionary<string, Sheep> Sheep { get; init; } = new Dictionary<string, Sheep>();

    /// <summary>
    /// The person's own quests (design 23 G16: the local list), by id; null when there are none, so a flock that
    /// never had one writes no field. Each belongs to a workspace of this core.
    /// </summary>
    public IReadOnlyDictionary<string, Quest>? Quests { get; init; }

    /// <summary>
    /// The tracker each workspace's quests also come from (design 23 G13), by workspace id; null when none follows one.
    /// Only where to read: the tracker's quests are read each time, never kept here.
    /// </summary>
    public IReadOnlyDictionary<string, QuestSource>? QuestSources { get; init; }

    /// <summary>
    /// Keepsakes (design 23 G10): cosmetic, each from one verified event (a pull request merged on a followed GitHub
    /// repository after the workspace began following it), by the event's id, so none is earned twice. Null when none.
    /// </summary>
    public IReadOnlyDictionary<string, Keepsake>? Keepsakes { get; init; }

    /// <summary>Keepsakes kept, the oldest going first.</summary>
    public const int KeepsakesKept = 500;

    /// <summary>Quests ticked done kept, the longest done going first; open ones are never dropped.</summary>
    public const int DoneQuestsKept = 100;

    /// <summary>The longest a quest's words may be.</summary>
    public const int QuestLength = 200;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; } // settable: System.Text.Json cannot fill extension data through init

    /// <summary>
    /// The sheep id a terminal has: its label, else the one it gets once it has reported (an agent spoke
    /// in it), else none. A new id is derived from the terminal itself (address and start time), so every
    /// viewer of the core gives it the same one and two viewers never make two sheep of one terminal.
    /// </summary>
    public static string? SheepIdOf(Terminal terminal) =>
        terminal.Labels.GetValueOrDefault(SheepLabel) is { Length: > 0 } id ? id
        : terminal.Reported ? NewId(terminal)
        : null;

    /// <summary>A terminal's own sheep id: 12 hex digits of SHA-256 over its address and start time.</summary>
    public static string NewId(Terminal terminal)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes($"{terminal.Address}@{terminal.CreatedMs}"), hash);
        return Convert.ToHexStringLower(hash[..6]);
    }

    /// <summary>Terminals that have a sheep but not yet its label, with the id to label them with.</summary>
    public static IEnumerable<(string Address, string Id)> Unlabelled(IEnumerable<Terminal> terminals) =>
        terminals.Where(t => !t.Labels.ContainsKey(SheepLabel) && SheepIdOf(t) is not null)
            .Select(t => (t.Address, SheepIdOf(t)!));

    /// <summary>
    /// Makes the flock match <paramref name="terminals"/>, every terminal of this core (live and ended):
    /// a sheep for each id seen (born when its first terminal started), each sheep's terminal now (a live
    /// one first, then the newest), the terminals it had before, and retirement for a sheep no terminal
    /// carries any more (time <paramref name="nowMs"/>; it comes back if one does again). A pure function
    /// of its inputs but the retirement time, so a viewer re-applying it after a conflict agrees.
    /// </summary>
    public FlockDocument Reconcile(IEnumerable<Terminal> terminals, long nowMs)
    {
        var byId = terminals.Select(t => (Id: SheepIdOf(t), Terminal: t)).Where(x => x.Id is not null)
            .GroupBy(x => x.Id!, x => x.Terminal).ToDictionary(g => g.Key, g => g.ToList());
        var sheep = Sheep.ToDictionary();
        var changed = false;

        foreach (var (id, carriers) in byId)
        {
            var now = carriers.OrderByDescending(t => t.IsLive).ThenByDescending(t => t.CreatedMs).First();
            var born = carriers.Min(t => t.CreatedMs);
            var next = sheep.GetValueOrDefault(id) is { } known ? known.At(now.Address) with { Retired = null }
                : new Sheep { Born = born, Address = now.Address };
            if (!next.Equals(sheep.GetValueOrDefault(id)))
                (sheep[id], changed) = (next, true);
        }

        foreach (var (id, gone) in sheep.Where(s => !byId.ContainsKey(s.Key) && s.Value.Retired is null).ToList())
            (sheep[id], changed) = (gone with { Retired = nowMs }, true);

        var retired = sheep.Where(s => s.Value.Retired is not null).OrderByDescending(s => s.Value.Retired).Skip(RetiredKept).ToList();
        foreach (var (id, _) in retired)
            (_, changed) = (sheep.Remove(id), true);

        return changed ? this with { Sheep = sheep } : this;
    }

    /// <summary>
    /// The flock with <paramref name="terminal"/>'s sheep in it, as <see cref="Reconcile"/> would add it (born when
    /// the terminal started, standing in it): naming a sheep the sync has not stored yet still names it. The
    /// same instance when it is there already or the terminal has no sheep.
    /// </summary>
    public FlockDocument Ensure(Terminal terminal) =>
        SheepIdOf(terminal) is { } id && !Sheep.ContainsKey(id)
            ? this with { Sheep = new Dictionary<string, Sheep>(Sheep) { [id] = new Sheep { Born = terminal.CreatedMs, Address = terminal.Address } } }
            : this;

    // ---- Editing the flock by hand: names, looks, quests, keepsakes, breeds -------------------------
    // Possible to delete (owner, D79, 2026-12-19): no part of the app calls these since the cutaway replaced the
    // Pastures that did; kept for now. The fields they write stay frozen in peguwire.flock either way.

    /// <summary>The longest a sheep's name may be (PR-18: the document stays within the core's size).</summary>
    public const int NameLength = 40;

    /// <summary>Names a sheep; blank drops the name, a long one is cut. The same instance for an unknown id or the same name.</summary>
    public FlockDocument WithName(string id, string? name)
    {
        if (Sheep.GetValueOrDefault(id) is not { } sheep)
            return this;
        var words = name?.Trim();
        var next = sheep with { Name = string.IsNullOrEmpty(words) ? null : words.Length > NameLength ? words[..NameLength] : words };
        return next.Equals(sheep) ? this : this with { Sheep = new Dictionary<string, Sheep>(Sheep) { [id] = next } };
    }

    /// <summary>
    /// Gives a sheep a look (its fleece's word: brown, black); null or blank is the sheet's white.
    /// The same instance for an unknown id or the same look.
    /// </summary>
    public FlockDocument WithLook(string id, string? look)
    {
        if (Sheep.GetValueOrDefault(id) is not { } sheep)
            return this;
        var next = sheep with { Look = string.IsNullOrWhiteSpace(look) ? null : look };
        return next.Equals(sheep) ? this : this with { Sheep = new Dictionary<string, Sheep>(Sheep) { [id] = next } };
    }

    /// <summary>A workspace's quests, open first (oldest first), then done (latest first).</summary>
    public IReadOnlyList<(string Id, Quest Quest)> QuestsOf(string workspace) =>
        [.. (Quests ?? new Dictionary<string, Quest>()).Where(q => q.Value.Workspace == workspace)
            .OrderBy(q => q.Value.Done is null ? 0 : 1).ThenBy(q => q.Value.Done is null ? q.Value.Created : -q.Value.Done!.Value)
            .ThenBy(q => q.Key, StringComparer.Ordinal).Select(q => (q.Key, q.Value))];

    /// <summary>The open quest given to sheep <paramref name="sheepId"/>, if any (the oldest, should there be several).</summary>
    public (string Id, Quest Quest)? QuestOfSheep(string sheepId) =>
        (Quests ?? new Dictionary<string, Quest>()).Where(q => q.Value.Sheep == sheepId && q.Value.Done is null)
            .OrderBy(q => q.Value.Created).Select(q => ((string, Quest)?)(q.Key, q.Value)).FirstOrDefault();

    /// <summary>A new quest in <paramref name="workspace"/>; blank words add nothing (the same instance), long ones are cut.</summary>
    public FlockDocument AddQuest(string id, string workspace, string? text, long nowMs)
    {
        if (string.IsNullOrWhiteSpace(text) || (Quests?.ContainsKey(id) ?? false))
            return this;
        var words = text.Trim();
        var quest = new Quest { Workspace = workspace, Text = words.Length > QuestLength ? words[..QuestLength] : words, Created = nowMs };
        return WithQuests(new Dictionary<string, Quest>(Quests ?? new Dictionary<string, Quest>()) { [id] = quest });
    }

    /// <summary>Ticks a quest done at <paramref name="doneMs"/>, or open again with null; done ones past <see cref="DoneQuestsKept"/> go.</summary>
    public FlockDocument WithQuestDone(string id, long? doneMs) =>
        Edit(id, q => q with { Done = doneMs });

    /// <summary>Gives a quest to a sheep, or to none with null.</summary>
    public FlockDocument WithQuestSheep(string id, string? sheepId) =>
        Edit(id, q => q with { Sheep = string.IsNullOrEmpty(sheepId) ? null : sheepId });

    /// <summary>
    /// Gives sheep <paramref name="sheepId"/> quest <paramref name="questId"/> (null: none), taking it off any other open
    /// quest first: a sheep is on one quest at a time.
    /// </summary>
    public FlockDocument GiveQuest(string sheepId, string? questId)
    {
        var next = this;
        foreach (var (id, quest) in Quests ?? new Dictionary<string, Quest>())
            if (quest.Sheep == sheepId && quest.Done is null && id != questId)
                next = next.WithQuestSheep(id, null);
        return questId is null ? next : next.WithQuestSheep(questId, sheepId);
    }

    /// <summary>The tracker <paramref name="workspace"/> follows; null when none.</summary>
    public QuestSource? QuestSourceOf(string workspace) => QuestSources?.GetValueOrDefault(workspace);

    /// <summary>Makes <paramref name="workspace"/> follow <paramref name="kind"/> at <paramref name="where"/>, or none with a null kind.</summary>
    public FlockDocument WithQuestSource(string workspace, string? kind, string? where, long sinceMs = 0)
    {
        var sources = new Dictionary<string, QuestSource>(QuestSources ?? new Dictionary<string, QuestSource>());
        if (kind is null || string.IsNullOrWhiteSpace(where))
        {
            if (!sources.Remove(workspace))
                return this;
        }
        else
        {
            var next = new QuestSource { Kind = kind, Where = where.Trim(), Since = sinceMs };
            if (sources.GetValueOrDefault(workspace) is { } now && now.Kind == next.Kind && now.Where == next.Where)
                return this;
            sources[workspace] = next;
        }
        return this with { QuestSources = sources.Count == 0 ? null : sources };
    }

    /// <summary>How many keepsakes <paramref name="workspace"/> has.</summary>
    public int KeepsakesOf(string workspace) => Keepsakes?.Count(k => k.Value.Workspace == workspace) ?? 0;

    /// <summary>
    /// Adds the keepsakes of <paramref name="earned"/> not kept yet (by event id: once each, ever); the same instance
    /// when every one is already there. Past <see cref="KeepsakesKept"/> the oldest go.
    /// </summary>
    public FlockDocument WithKeepsakes(IEnumerable<(string Id, Keepsake Keepsake)> earned)
    {
        var keepsakes = new Dictionary<string, Keepsake>(Keepsakes ?? new Dictionary<string, Keepsake>());
        var added = false;
        foreach (var (id, keepsake) in earned)
            added |= keepsakes.TryAdd(id, keepsake);
        if (!added)
            return this;
        foreach (var (old, _) in keepsakes.OrderByDescending(k => k.Value.At).Skip(KeepsakesKept).ToList())
            keepsakes.Remove(old);
        return this with { Keepsakes = keepsakes };
    }

    /// <summary>Takes a quest off the list. The same instance for an unknown id.</summary>
    public FlockDocument WithoutQuest(string id)
    {
        if (Quests is null || !Quests.ContainsKey(id))
            return this;
        var quests = new Dictionary<string, Quest>(Quests);
        quests.Remove(id);
        return WithQuests(quests);
    }

    FlockDocument Edit(string id, Func<Quest, Quest> change)
    {
        if (Quests?.GetValueOrDefault(id) is not { } quest)
            return this;
        var next = change(quest);
        return next.Equals(quest) ? this : WithQuests(new Dictionary<string, Quest>(Quests) { [id] = next });
    }

    FlockDocument WithQuests(Dictionary<string, Quest> quests)
    {
        foreach (var (old, _) in quests.Where(q => q.Value.Done is not null).OrderByDescending(q => q.Value.Done).Skip(DoneQuestsKept).ToList())
            quests.Remove(old);
        return this with { Quests = quests.Count == 0 ? null : quests };
    }

    /// <summary>Gives a sheep a breed (<c>curly</c>, <c>blackface</c>); null or blank is plain. The same instance for an unknown id or the same breed.</summary>
    public FlockDocument WithBreed(string id, string? breed)
    {
        if (Sheep.GetValueOrDefault(id) is not { } sheep)
            return this;
        var next = sheep with { Breed = string.IsNullOrWhiteSpace(breed) ? null : breed };
        return next.Equals(sheep) ? this : this with { Sheep = new Dictionary<string, Sheep>(Sheep) { [id] = next } };
    }

    // ---- End of the editing no part of the app calls (D79) ----------------------------------------

    /// <summary>The document a core holds: JSON null (never written) is empty.</summary>
    public static FlockDocument Parse(JsonElement value) =>
        value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
            ? Empty
            : value.Deserialize(FlockJsonContext.Default.FlockDocument) is { } document ? document.Filled() : Empty;

    // The source generator passes null for a field the JSON leaves out, over the initializer's default.
    FlockDocument Filled() => this with
    {
        Sheep = (Sheep ?? new Dictionary<string, Sheep>()).Where(s => s.Value is not null)
            .ToDictionary(s => s.Key, s => s.Value with { Address = s.Value.Address ?? "" }),
        Quests = Quests?.Where(q => q.Value is { Text: not null, Workspace: not null }).ToDictionary(q => q.Key, q => q.Value) is { Count: > 0 } quests ? quests : null,
        QuestSources = QuestSources?.Where(q => q.Value is { Kind: not null, Where: not null }).ToDictionary(q => q.Key, q => q.Value) is { Count: > 0 } sources ? sources : null,
        Keepsakes = Keepsakes?.Where(k => k.Value is { Workspace: not null }).ToDictionary(k => k.Key, k => k.Value) is { Count: > 0 } kept ? kept : null,
    };

    public JsonElement ToJson() => JsonSerializer.SerializeToElement(this, FlockJsonContext.Default.FlockDocument);

    public bool Equals(FlockDocument? other) =>
        other is not null && V == other.V && Sheep.Count == other.Sheep.Count
        && Sheep.All(s => other.Sheep.TryGetValue(s.Key, out var o) && s.Value.Equals(o))
        && (Quests?.Count ?? 0) == (other.Quests?.Count ?? 0)
        && (Quests ?? new Dictionary<string, Quest>()).All(q => other.Quests!.TryGetValue(q.Key, out var o) && q.Value.Equals(o))
        && (QuestSources?.Count ?? 0) == (other.QuestSources?.Count ?? 0)
        && (QuestSources ?? new Dictionary<string, QuestSource>()).All(q => other.QuestSources!.TryGetValue(q.Key, out var o) && q.Value.Kind == o.Kind && q.Value.Where == o.Where && q.Value.Since == o.Since)
        && (Keepsakes?.Count ?? 0) == (other.Keepsakes?.Count ?? 0)
        && (Keepsakes ?? new Dictionary<string, Keepsake>()).Keys.All(k => other.Keepsakes!.ContainsKey(k));

    public override int GetHashCode() => HashCode.Combine(V, Sheep.Count);
}

/// <summary>One sheep (a logical agent) in <see cref="FlockDocument"/>. Numbers, ids and the person's own words (name, look) only.</summary>
public sealed record Sheep
{
    /// <summary>When its first terminal started, ms since the Unix epoch.</summary>
    public long Born { get; init; }

    /// <summary>The terminal it is now (live first, else the newest ended: the barn).</summary>
    public string Address { get; init; } = "";

    /// <summary>Terminals it was before, oldest first (<i>Start again</i>), at most <see cref="FlockDocument.PastKept"/>.</summary>
    public IReadOnlyList<string>? Past { get; init; }

    /// <summary>The name the person gave it; null: shown by its terminal's name.</summary>
    public string? Name { get; init; }

    /// <summary>When no terminal carried it any more (ms); null while one does.</summary>
    public long? Retired { get; init; }

    /// <summary>Its look, picked on its card: a fleece's word (<c>brown</c>, <c>black</c>); null is white. Frozen once published; a word a build does not know is drawn white and kept.</summary>
    public string? Look { get; init; }

    /// <summary>Its breed, picked on its card: <c>curly</c> or <c>blackface</c>; null is plain. Frozen once published; a word a build does not know is drawn plain and kept.</summary>
    public string? Breed { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>This sheep in terminal <paramref name="address"/>, the one before added to <see cref="Past"/>.</summary>
    internal Sheep At(string address) =>
        address == Address ? this
        : this with { Address = address, Past = [.. (Past ?? []).Where(a => a != address).Append(Address).Where(a => a.Length > 0).TakeLast(FlockDocument.PastKept)] };

    public bool Equals(Sheep? other) =>
        other is not null && Born == other.Born && Address == other.Address && Name == other.Name && Retired == other.Retired && Look == other.Look && Breed == other.Breed
        && (Past ?? []).SequenceEqual(other.Past ?? []) && ReferenceEquals(Extra, other.Extra);

    public override int GetHashCode() => HashCode.Combine(Born, Address, Name, Retired);
}

/// <summary>
/// One of the person's own quests (design 23 G16): their words, the workspace it belongs to, and the sheep it was given
/// to. Ticked done by the person, so it earns nothing (G10). Kept with the flock, so every viewer of the core sees it.
/// </summary>
public sealed record Quest
{
    /// <summary>The workspace (layout document id) it belongs to.</summary>
    public string Workspace { get; init; } = "";

    /// <summary>The person's own words for it.</summary>
    public string Text { get; init; } = "";

    /// <summary>When it was added, ms since the Unix epoch.</summary>
    public long Created { get; init; }

    /// <summary>The sheep it was given to; null: none.</summary>
    public string? Sheep { get; init; }

    /// <summary>When the person ticked it done (ms); null while open.</summary>
    public long? Done { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    public bool Equals(Quest? other) =>
        other is not null && Workspace == other.Workspace && Text == other.Text && Created == other.Created
        && Sheep == other.Sheep && Done == other.Done && ReferenceEquals(Extra, other.Extra);

    public override int GetHashCode() => HashCode.Combine(Workspace, Text, Created, Sheep, Done);
}

/// <summary>Where a workspace's tracker quests are read (design 23 G13): the tracker's word and its place there (GitHub: <c>owner/name</c>).</summary>
public sealed record QuestSource
{
    /// <summary>The tracker (<see cref="IQuestSource.Kind"/>); one this build does not know is kept, not read.</summary>
    public string Kind { get; init; } = "";

    /// <summary>Its place in the tracker.</summary>
    public string Where { get; init; } = "";

    /// <summary>When the workspace began following it (ms): only events after it earn keepsakes, never its history.</summary>
    public long Since { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>
/// A keepsake (design 23 G10): cosmetic, from one verified event, kept once. Earns nothing else: no points, no level.
/// Its id says the event (<c>github:owner/name#pr12</c>); no title is kept, as an agent may have written it.
/// </summary>
public sealed record Keepsake
{
    /// <summary>The workspace whose followed repository it came from.</summary>
    public string Workspace { get; init; } = "";

    /// <summary>When the event happened there (ms), not when Peguwire saw it.</summary>
    public long At { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(FlockDocument))]
internal sealed partial class FlockJsonContext : JsonSerializerContext;
