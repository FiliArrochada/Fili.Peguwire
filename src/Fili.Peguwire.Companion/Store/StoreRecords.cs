using System.Text.Json.Serialization;

namespace Fili.Peguwire.Companion.Store;

/// <summary>Who made a note (FR-31): the person, or the person copying it from a conversation.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<NoteSource>))]
public enum NoteSource
{
    Person,
    Conversation,
}

/// <summary>A note: written only by the person (FR-21), with its source and when it was made and last edited (Unix ms).</summary>
public sealed record Note
{
    public required string Id { get; init; }

    public required string Text { get; init; }

    public NoteSource Source { get; init; }

    public long Made { get; init; }

    public long? Edited { get; init; }
}

/// <summary>What one entry of a conversation records: only what the person saw (ADR-0026).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EntryKind>))]
public enum EntryKind
{
    /// <summary>The person's words.</summary>
    Asked,

    /// <summary>The companion's answer, as shown.</summary>
    Answered,

    /// <summary>A tool the brain used: its name and outcome, never its arguments or result.</summary>
    Tool,

    /// <summary>A plan the brain proposed: its id.</summary>
    Proposed,

    /// <summary>The turn failed: a typed reason, in words when shown.</summary>
    Failed,

    /// <summary>The person stopped the turn.</summary>
    Stopped,
}

/// <summary>What a brain reported a turn cost (FR-11): its own numbers, never an invented figure.</summary>
public sealed record ReportedUsage
{
    public long? InputTokens { get; init; }

    public long? OutputTokens { get; init; }

    /// <summary>The cost in US dollars, as the brain reported it.</summary>
    public double? CostUsd { get; init; }
}

/// <summary>One entry. <see cref="Text"/> is the person's words or the answer shown; <see cref="Tool"/> a tool's name.</summary>
public sealed record ConversationEntry
{
    public long At { get; init; }

    public EntryKind Kind { get; init; }

    public string? Text { get; init; }

    public string? Tool { get; init; }

    /// <summary>A tool's outcome word (<c>ok</c>, <c>refused</c>, <c>error</c>) or a failure's typed reason.</summary>
    public string? Outcome { get; init; }

    public string? Plan { get; init; }

    public ReportedUsage? Usage { get; init; }
}

/// <summary>A conversation: its id, when it began, the brain kind that answered, and its entries in order.</summary>
public sealed record Conversation
{
    public required string Id { get; init; }

    public long Started { get; init; }

    public required string Brain { get; init; }

    public List<ConversationEntry> Entries { get; init; } = [];
}

/// <summary>The notes file, version 1.</summary>
internal sealed record NotesFile
{
    public int V { get; init; } = 1;

    public List<Note> Notes { get; init; } = [];
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true)]
[JsonSerializable(typeof(NotesFile))]
[JsonSerializable(typeof(Conversation))]
internal sealed partial class StoreJson : JsonSerializerContext;
