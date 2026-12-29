using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fili.Peguwire.Workspaces;

/// <summary>
/// Core document <c>peguwire.mail</c> (design 35 §4 item 3): messages agents leave for terminals on this core,
/// a lead's tasks and its agents' reports. Each is kept until the terminal it is for reads it (<c>inbox</c>), or
/// for <see cref="Lifetime"/>, and at most <see cref="MaxMessages"/> at once, oldest dropped first. A message
/// is an agent's words: data to whoever reads it, never the person's approval, shown as written, never logged.
/// Name and fields frozen once published.
/// </summary>
public sealed record MailDocument
{
    /// <summary>The core document's name.</summary>
    public const string Name = "peguwire.mail";

    /// <summary>The version this build reads and writes. A higher one is never written.</summary>
    public const int SupportedVersion = 1;

    /// <summary>The longest text kept, in characters: a report or a task, not a file.</summary>
    public const int MaxText = 2000;

    /// <summary>The most messages kept on one core.</summary>
    public const int MaxMessages = 200;

    /// <summary>How long an unread message is kept.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    /// <summary>The kinds a message may be.</summary>
    public static readonly string[] Kinds = ["report", "task"];

    /// <summary>
    /// <see cref="MailMessage.From"/> of the one message Peguwire itself writes: the person's answer to a question a terminal
    /// asked (design 39 Â§3, D117). Anyone with the core can write it too, so it is only ever a record of a choice among
    /// what that terminal asked (C19), never approval.
    /// </summary>
    public const string Person = "person";

    /// <summary><see cref="MailMessage.Kind"/> of the person's answer. Not one <c>peguwire mail</c> sends (<see cref="Kinds"/>).</summary>
    public const string Answer = "answer";

    /// <summary>The states a message may carry.</summary>
    public static readonly string[] States = ["done", "blocked", "waiting", "script"];

    /// <summary>An empty document, as when the core has never stored one.</summary>
    public static readonly MailDocument Empty = new();

    /// <summary>Version.</summary>
    [JsonPropertyName("v")]
    public int V { get; init; } = SupportedVersion;

    /// <summary>The messages, oldest first.</summary>
    [JsonPropertyName("messages")]
    public IReadOnlyList<MailMessage> Messages { get; init; } = [];

    /// <summary>Fields a newer build wrote, kept on every write.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>True when this build may write it (never one a newer build wrote).</summary>
    [JsonIgnore]
    public bool Writable => V <= SupportedVersion;

    /// <summary>
    /// This document with <paramref name="message"/> added (its text cut to <see cref="MaxText"/>), messages
    /// older than <see cref="Lifetime"/> at <paramref name="now"/> dropped, and the oldest dropped beyond
    /// <see cref="MaxMessages"/>.
    /// </summary>
    public MailDocument With(MailMessage message, long now)
    {
        var text = message.Text.Length > MaxText ? message.Text[..MaxText] : message.Text;
        var kept = Fresh(now).Append(message with { Text = text }).ToList();
        return this with { Messages = kept.Skip(Math.Max(0, kept.Count - MaxMessages)).ToList() };
    }

    /// <summary>The messages <paramref name="isFor"/> takes, unexpired at <paramref name="now"/>, oldest first.</summary>
    public IReadOnlyList<MailMessage> For(Func<MailMessage, bool> isFor, long now) => Fresh(now).Where(isFor).ToList();

    /// <summary>This document without the messages <paramref name="ids"/> and without expired ones.</summary>
    public MailDocument Without(IReadOnlyCollection<string> ids, long now) =>
        this with { Messages = Fresh(now).Where(m => !ids.Contains(m.Id)).ToList() };

    IEnumerable<MailMessage> Fresh(long now) => Messages.Where(m => now - m.At < (long)Lifetime.TotalMilliseconds);

    /// <summary>The stored value read leniently: never written yet is empty; unreadable is never overwritten.</summary>
    public static MailDocument Parse(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            return Empty;
        try
        {
            var read = value.Deserialize(MailJsonContext.Default.MailDocument) ?? Empty;
            // The generator writes null over a default the JSON omits: a message without its id, recipient or text is
            // dropped, and one without a kind is a report.
            var messages = (read.Messages ?? [])
                .Where(m => m is { Id.Length: > 0, To.Length: > 0, Text: not null })
                .Select(m => m.Kind is null ? m with { Kind = "report" } : m)
                .ToList();
            return read with { Messages = messages };
        }
        catch (JsonException)
        {
            return Empty with { V = int.MaxValue };
        }
    }

    /// <summary>The value to store.</summary>
    public JsonElement ToJson() => JsonSerializer.SerializeToElement(this, MailJsonContext.Default.MailDocument);
}

/// <summary>
/// One message: who it is for (<see cref="To"/>, a role or an address, resolved when it is read), who sent it,
/// when, what kind, an optional state, and the sender's words.
/// </summary>
public sealed record MailMessage
{
    /// <summary>Unique within the document.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>A role (<c>lead</c>, as <see cref="TerminalRoles"/>) or a terminal's address (<c>t7</c>).</summary>
    [JsonPropertyName("to")]
    public string To { get; init; } = "";

    /// <summary>The sending terminal's address, when it ran in one.</summary>
    [JsonPropertyName("from")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? From { get; init; }

    /// <summary>The sending terminal's role then, when it had one.</summary>
    [JsonPropertyName("from_role")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FromRole { get; init; }

    /// <summary>The computer it came from, when another computer's terminal sent it (that computer's own name; display only).</summary>
    [JsonPropertyName("from_computer")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FromComputer { get; init; }

    /// <summary>When it was sent, Unix milliseconds.</summary>
    [JsonPropertyName("at")]
    public long At { get; init; }

    /// <summary>One of <see cref="MailDocument.Kinds"/>.</summary>
    [JsonPropertyName("kind")]
    public string Kind { get; init; } = "report";

    /// <summary>One of <see cref="MailDocument.States"/>, or null.</summary>
    [JsonPropertyName("state")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? State { get; init; }

    /// <summary>The sender's words, plain text, at most <see cref="MailDocument.MaxText"/> characters.</summary>
    [JsonPropertyName("text")]
    public string Text { get; init; } = "";

    /// <summary>For an answer (<see cref="MailDocument.Answer"/>): the question it answers, as it was asked.</summary>
    [JsonPropertyName("re")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Re { get; init; }

    /// <summary>Fields a newer build wrote.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

[JsonSerializable(typeof(MailDocument))]
internal sealed partial class MailJsonContext : JsonSerializerContext;
