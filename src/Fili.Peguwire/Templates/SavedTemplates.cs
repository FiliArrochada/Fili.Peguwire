using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Templates;

/// <summary>
/// The person's saved templates (design 33 §4.5), core document <c>peguwire.templates</c> on every computer, kept in
/// step by Peguwire: a copy on each core, merged template by template, the newer <see cref="SavedTemplate.Updated"/>
/// winning. A deletion stays as a marker, so an older copy elsewhere does not bring the template back.
/// Read leniently: a template this build cannot read is kept as it is, never dropped or rewritten.
/// </summary>
public sealed record SavedTemplatesDocument
{
    /// <summary>The core document's name. Frozen once published.</summary>
    public const string Name = "peguwire.templates";

    /// <summary>The version this build reads and writes. A higher one is shown but never written.</summary>
    public const int SupportedVersion = 1;

    public static readonly SavedTemplatesDocument Empty = new();

    public int V { get; init; } = SupportedVersion;

    /// <summary>Every template and deletion marker, by id.</summary>
    public IReadOnlyDictionary<string, SavedTemplate> Templates { get; init; } = new Dictionary<string, SavedTemplate>();

    /// <summary>Entries this build could not read, by id, kept as they were.</summary>
    public IReadOnlyDictionary<string, JsonElement> Unread { get; init; } = new Dictionary<string, JsonElement>();

    /// <summary>Fields this build does not know, kept.</summary>
    public IReadOnlyDictionary<string, JsonElement> Extra { get; init; } = new Dictionary<string, JsonElement>();

    /// <summary>The templates to offer, by name: deletion markers left out.</summary>
    public IReadOnlyList<SavedTemplate> Shown =>
        Templates.Values.Where(t => !t.Deleted).OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(t => t.Id, StringComparer.Ordinal).ToList();

    /// <summary>
    /// <paramref name="template"/> saved, dated after both now and the copy it replaces, so an edit always wins over
    /// what it edited even where this computer's clock is behind the one that last saved it.
    /// </summary>
    public SavedTemplatesDocument Save(SavedTemplate template, long now)
    {
        var before = Templates.GetValueOrDefault(template.Id)?.Updated ?? 0;
        var saved = template with { Updated = Math.Max(now, before + 1), Deleted = false };
        return this with { Templates = new Dictionary<string, SavedTemplate>(Templates) { [saved.Id] = saved } };
    }

    /// <summary>Template <paramref name="id"/> deleted: a marker with its id and time only, so no copy brings it back.</summary>
    public SavedTemplatesDocument Delete(string id, long now)
    {
        if (Templates.GetValueOrDefault(id) is not { Deleted: false } template)
            return this;
        var marker = new SavedTemplate { Id = id, Updated = Math.Max(now, template.Updated + 1), Deleted = true };
        return this with { Templates = new Dictionary<string, SavedTemplate>(Templates) { [id] = marker } };
    }

    /// <summary>
    /// This copy and <paramref name="other"/> as one: per id, the newer wins; at the same time a deletion wins, then
    /// the larger JSON, so every computer reaches the same document whichever order copies meet in. Unknown fields
    /// and unread entries are kept from both. <see cref="V"/> stays this copy's (a newer one is never merged into).
    /// </summary>
    public SavedTemplatesDocument Merge(SavedTemplatesDocument other)
    {
        var templates = new Dictionary<string, SavedTemplate>(Templates);
        foreach (var (id, theirs) in other.Templates)
            if (!templates.TryGetValue(id, out var ours) || Wins(theirs, ours))
                templates[id] = theirs;
        var unread = Union(Unread, other.Unread);
        foreach (var id in templates.Keys)
            unread.Remove(id);
        return this with { Templates = templates, Unread = unread, Extra = Union(Extra, other.Extra) };
    }

    /// <summary>Both, a key held differently taking the larger JSON: the same whichever side is which.</summary>
    static Dictionary<string, JsonElement> Union(IReadOnlyDictionary<string, JsonElement> a, IReadOnlyDictionary<string, JsonElement> b)
    {
        var union = new Dictionary<string, JsonElement>(a);
        foreach (var (key, value) in b)
            if (!union.TryGetValue(key, out var held) || string.CompareOrdinal(value.GetRawText(), held.GetRawText()) > 0)
                union[key] = value;
        return union;
    }

    /// <summary>Whether <paramref name="a"/> wins over <paramref name="b"/> (same id).</summary>
    internal static bool Wins(SavedTemplate a, SavedTemplate b) =>
        a.Updated != b.Updated ? a.Updated > b.Updated
        : a.Deleted != b.Deleted ? a.Deleted
        : string.CompareOrdinal(a.ToJson().GetRawText(), b.ToJson().GetRawText()) > 0;

    /// <summary>
    /// Whether this build can read <paramref name="value"/> without losing anything when it writes it back: never
    /// written, or an object whose <c>v</c> and <c>templates</c>, where present, have their shapes.
    /// </summary>
    public static bool Readable(JsonElement value) =>
        value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
        || value.ValueKind == JsonValueKind.Object
           && (!value.TryGetProperty("v", out var v) || v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out _))
           && (!value.TryGetProperty("templates", out var t) || t.ValueKind == JsonValueKind.Object);

    /// <summary>The document a core holds: JSON null (never written), or anything not an object, is empty.</summary>
    public static SavedTemplatesDocument Parse(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            return Empty;
        var v = SupportedVersion;
        var templates = new Dictionary<string, SavedTemplate>();
        var unread = new Dictionary<string, JsonElement>();
        var extra = new Dictionary<string, JsonElement>();
        foreach (var property in value.EnumerateObject())
        {
            switch (property.Name)
            {
                case "v" when property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out var read):
                    v = read;
                    break;
                case "templates" when property.Value.ValueKind == JsonValueKind.Object:
                    foreach (var entry in property.Value.EnumerateObject())
                        if (SavedTemplate.TryRead(entry.Name, entry.Value) is { } template)
                            templates[entry.Name] = template;
                        else
                            unread[entry.Name] = entry.Value.Clone();
                    break;
                default:
                    extra[property.Name] = property.Value.Clone();
                    break;
            }
        }

        return new SavedTemplatesDocument { V = v, Templates = templates, Unread = unread, Extra = extra };
    }

    public JsonElement ToJson()
    {
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("v", V);
            writer.WriteStartObject("templates");
            foreach (var (id, template) in Templates.OrderBy(t => t.Key, StringComparer.Ordinal))
            {
                writer.WritePropertyName(id);
                template.ToJson().WriteTo(writer);
            }
            foreach (var (id, value) in Unread.Where(u => !Templates.ContainsKey(u.Key)).OrderBy(u => u.Key, StringComparer.Ordinal))
            {
                writer.WritePropertyName(id);
                value.WriteTo(writer);
            }
            writer.WriteEndObject();
            foreach (var (key, value) in Extra.Where(e => e.Key is not ("v" or "templates")).OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                writer.WritePropertyName(key);
                value.WriteTo(writer);
            }
            writer.WriteEndObject();
        }

        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return document.RootElement.Clone();
    }

    /// <summary>The same document, as stored: every template, marker, unread entry and unknown field.</summary>
    public bool SameAs(SavedTemplatesDocument other) => JsonElement.DeepEquals(ToJson(), other.ToJson());
}

/// <summary>
/// One saved template: a name, a description, the agent (its reporting name, <see cref="Agents.AgentSessions"/>), options
/// and standing instructions. No folder and no computer: it is reused anywhere, as a built-in one is.
/// </summary>
public sealed record SavedTemplate
{
    /// <summary>Its id, made once when it is first saved; the key it is merged by.</summary>
    [JsonIgnore]
    public string Id { get; init; } = "";

    public string Name { get; init; } = "";

    public string? Description { get; init; }

    /// <summary>The agent it starts (a reporting name, <c>claude</c>); one this build does not know is kept, not offered.</summary>
    public string Agent { get; init; } = "";

    /// <summary>Options after the agent's program, as typed.</summary>
    public string? Options { get; init; }

    /// <summary>Standing instructions, sent before the task.</summary>
    public string? Instructions { get; init; }

    /// <summary>When it was last saved or deleted, ms since the Unix epoch: the newer copy wins.</summary>
    public long Updated { get; init; }

    /// <summary>A deletion marker: only its id and <see cref="Updated"/> are kept.</summary>
    public bool Deleted { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; } // settable: System.Text.Json cannot fill extension data through init

    /// <summary>A new template's id.</summary>
    public static string NewId() => Guid.NewGuid().ToString("N");

    internal static SavedTemplate? TryRead(string id, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object || id.Length == 0)
            return null;
        try
        {
            if (value.Deserialize(SavedTemplatesJson.Default.SavedTemplate) is not { } read)
                return null;
            read = read with { Id = id, Name = read.Name ?? "", Agent = read.Agent ?? "" };
            return read.Deleted || read.Name.Length > 0 ? read : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal JsonElement ToJson() => JsonSerializer.SerializeToElement(this, SavedTemplatesJson.Default.SavedTemplate);
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
[JsonSerializable(typeof(SavedTemplate))]
internal sealed partial class SavedTemplatesJson : JsonSerializerContext;
