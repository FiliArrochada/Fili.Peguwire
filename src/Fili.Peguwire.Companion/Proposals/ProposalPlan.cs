using System.Buffers;
using System.Security.Cryptography;
using System.Text.Json;

namespace Fili.Peguwire.Companion.Proposals;

/// <summary>
/// Something the companion would have done, waiting for the person (D7, ADR-0030). A plan never acts: the
/// app's dialogs show it word for word and act only on the person's button (<see cref="ConsentGate"/>).
/// There is no plan that ends, removes or stops anything (FR-22): only these two kinds exist.
/// </summary>
public abstract record ProposalPlan
{
    /// <summary>The computer's core id.</summary>
    public required string Computer { get; init; }

    /// <summary>The plan's canonical form, the bytes its hash is taken over. Frozen once published (format 1).</summary>
    public byte[] Canonical()
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteNumber("v", 1);
            Write(w);
            w.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>SHA-256 of <see cref="Canonical"/>, lowercase hex: what a confirmation must carry.</summary>
    public string Hash() => Convert.ToHexStringLower(SHA256.HashData(Canonical()));

    private protected abstract void Write(Utf8JsonWriter w);
}

/// <summary>
/// A delegation (FR-4, FR-32): start <see cref="Agent"/> on <see cref="Task"/> in a new terminal in
/// <see cref="Folder"/>, which code resolved from an open terminal of that computer (never a path the brain
/// gave), with <see cref="CommandLine"/>, built under the app's shell rule.
/// </summary>
public sealed record StartPlan : ProposalPlan
{
    public required string Folder { get; init; }

    public required string Agent { get; init; }

    public required string Task { get; init; }

    public required string CommandLine { get; init; }

    private protected override void Write(Utf8JsonWriter w)
    {
        w.WriteString("kind", "start");
        w.WriteString("computer", Computer);
        w.WriteString("folder", Folder);
        w.WriteString("agent", Agent);
        w.WriteString("task", Task);
        w.WriteString("command", CommandLine);
    }
}

/// <summary>
/// A suggested answer to an agent that needs the person (FR-6, as changed in phase 3): <see cref="Text"/>,
/// shown beside the terminal at <see cref="Address"/> that started at <see cref="Started"/>, whose agent
/// record reported <see cref="Seq"/>, for the person to answer there themselves. Nothing is ever typed:
/// an agent's prompt is a menu whose Enter takes the highlighted option, whatever was typed (16 § Record).
/// All three must still hold, read live, when the person presses the dialog's button.
/// </summary>
public sealed record AnswerPlan : ProposalPlan
{
    public required string Address { get; init; }

    /// <summary>The terminal's start (Unix ms): an address reused by a new terminal is another target.</summary>
    public required long Started { get; init; }

    public required long Seq { get; init; }

    /// <summary>The agent the record names: what the dialog says it "reports itself as".</summary>
    public required string Agent { get; init; }

    /// <summary>What the record said it is blocked on (permission, question, auth), when it said.</summary>
    public string? Kind { get; init; }

    public required string Text { get; init; }

    private protected override void Write(Utf8JsonWriter w)
    {
        w.WriteString("kind", "answer");
        w.WriteString("computer", Computer);
        w.WriteString("address", Address);
        w.WriteNumber("started", Started);
        w.WriteNumber("seq", Seq);
        w.WriteString("agent", Agent);
        w.WriteString("text", Text);
    }
}
