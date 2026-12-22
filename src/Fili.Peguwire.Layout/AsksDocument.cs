using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Workspaces;

/// <summary>
/// Core document <c>peguwire.asks</c> (design 21 §5): an agent asking the person to look at a terminal,
/// one open ask per terminal (owner, 2026-12-14: a new one replaces its last), which every viewer of that
/// core shows as a notice until someone shows or dismisses it. Name and fields frozen once published.
/// A note is the agent's own words: shown as plain text, never translated, never logged.
/// </summary>
public sealed record AsksDocument
{
    /// <summary>The core document's name.</summary>
    public const string Name = "peguwire.asks";

    /// <summary>The version this build reads and writes. A higher one is shown but never written.</summary>
    public const int SupportedVersion = 1;

    /// <summary>The longest note kept, in characters: a notice is a line, not a report.</summary>
    public const int MaxNote = 200;

    /// <summary>An empty document, as when the core has never stored one.</summary>
    public static readonly AsksDocument Empty = new();

    /// <summary>Version.</summary>
    [JsonPropertyName("v")]
    public int V { get; init; } = SupportedVersion;

    /// <summary>Open asks, by terminal address.</summary>
    [JsonPropertyName("asks")]
    public IReadOnlyDictionary<string, Ask> Asks { get; init; } = new Dictionary<string, Ask>();

    /// <summary>Fields a newer build wrote, kept on every write.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>True when this build may write it (never one a newer build wrote).</summary>
    [JsonIgnore]
    public bool Writable => V <= SupportedVersion;

    /// <summary>This document with <paramref name="address"/>'s ask set to <paramref name="ask"/>, replacing its last; null clears it.</summary>
    public AsksDocument With(string address, Ask? ask)
    {
        var asks = new Dictionary<string, Ask>(Asks);
        if (ask is null)
            asks.Remove(address);
        else
            asks[address] = ask with { Note = Trimmed(ask.Note, MaxNote), Link = Trimmed(ask.Link, MaxComputer), Unlink = Trimmed(ask.Unlink, MaxComputer) };
        return this with { Asks = asks };
    }

    /// <summary>The longest computer name a link request keeps: a computer's name, never a message.</summary>
    public const int MaxComputer = 64;

    static string? Trimmed(string? text, int max) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim() is var t && t.Length > max ? t[..max] : text.Trim();

    /// <summary>The stored value read leniently: never written yet, or not one this build reads, is empty.</summary>
    public static AsksDocument Parse(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            return Empty;
        try
        {
            var read = value.Deserialize(AsksJsonContext.Default.AsksDocument) ?? Empty;
            // The generator writes null over a default the JSON omits.
            return read.Asks is null ? read with { Asks = new Dictionary<string, Ask>() } : read;
        }
        catch (JsonException)
        {
            return Empty with { V = int.MaxValue }; // unreadable: never overwritten
        }
    }

    /// <summary>The value to store.</summary>
    public JsonElement ToJson() => JsonSerializer.SerializeToElement(this, AsksJsonContext.Default.AsksDocument);
}

/// <summary>One ask: when (Unix ms), who asked (the asking terminal's address, when known) and an optional note.</summary>
public sealed record Ask
{
    /// <summary>When it was asked, Unix milliseconds.</summary>
    [JsonPropertyName("at")]
    public long At { get; init; }

    /// <summary>The terminal that asked, when the command ran in one.</summary>
    [JsonPropertyName("by")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? By { get; init; }

    /// <summary>The agent's note, plain text, at most <see cref="AsksDocument.MaxNote"/> characters.</summary>
    [JsonPropertyName("note")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; init; }

    /// <summary>
    /// <c>peguwire link</c> (design 21 §10.3): the joined computer the asking agent wants this computer's
    /// terminals to reach. A request only: the person links it in Peguwire, behind the same confirmation as
    /// *Get access*. Then the ask is keyed by the asking terminal. Agent-given text: shown as written.
    /// </summary>
    [JsonPropertyName("link")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Link { get; init; }

    /// <summary><c>peguwire unlink</c>: the computer the asking agent wants this computer's terminals to stop reaching.</summary>
    [JsonPropertyName("unlink")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Unlink { get; init; }

    /// <summary>The computer a link or unlink request names; null for an ask to look.</summary>
    [JsonIgnore]
    public string? Computer => Link ?? Unlink;

    /// <summary>Fields a newer build wrote.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

[JsonSerializable(typeof(AsksDocument))]
internal sealed partial class AsksJsonContext : JsonSerializerContext;
