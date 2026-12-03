using System.Text.Json;
using System.Text.RegularExpressions;

namespace Fili.Peguwire.Command.Reporting;

/// <summary>
/// Keeps each terminal's last record, so a call that changes nothing sets nothing, and which of them is
/// on the terminal's label already.
/// </summary>
internal interface IRecordStore
{
    /// <summary>
    /// Runs <paramref name="update"/> on the stored record (null when none) under a lock; a non-null result
    /// is stored. Only file work is done under it, so another call waits milliseconds; one that cannot
    /// have it soon changes nothing rather than write without it.
    /// </summary>
    void Update(string key, Func<AgentRecord?, AgentRecord?> update);

    /// <summary>
    /// Puts the newest stored record on the label through <paramref name="label"/> unless it is there
    /// already, under a lock of its own so labels go on in order (a slow <c>hc label</c> never holds
    /// <see cref="Update"/>); one that failed is tried again by the next call.
    /// </summary>
    void Publish(string key, Func<AgentRecord, bool> label);
}

/// <summary>Sets a label on a terminal; true when it was set.</summary>
internal interface ILabelSink
{
    bool Set(string terminal, string key, string value);
}

/// <summary>Writes an OSC 7501 status for an agent that reports none itself.</summary>
internal interface IStatusOut
{
    void Write(string state, string? kind, string app);
}

/// <summary>
/// One call: the agent's adapter makes the record from the last one and the call; when anything but
/// the sequence and time changed it goes on the terminal as label <see cref="AgentRecord.Label"/>.
/// Outside a Herdr Core terminal (no <c>HC_TERMINAL_ID</c>) nothing happens. A turn's end of a session
/// with an id also goes into the history document (<paramref name="history"/>, design 22 step 5).
/// </summary>
internal sealed partial class Reporter(IAgentFiles files, IRecordStore store, ILabelSink labels, IStatusOut status, IHistorySink? history = null)
{
    public static readonly IReadOnlyDictionary<string, IAgentAdapter> Adapters =
        new IAgentAdapter[] { new ClaudeAdapter(), new CodexAdapter(), new GeminiAdapter(), new OpenCodeAdapter(), new CopilotAdapter() }
            .ToDictionary(a => a.Agent);

    public void Report(IAgentAdapter adapter, ReportInput input)
    {
        var terminal = files.Env("HC_TERMINAL_ID");
        if (string.IsNullOrEmpty(terminal)) return;

        string? state = null, kind = null;
        AgentRecord? ended = null;
        long? turnMs = null;
        var endsTurn = adapter.EndsTurn(input);
        var key = $"{files.Env("HC_SESSION") ?? "default"}-{terminal}";
        store.Update(key, stored =>
        {
            var session = Id(adapter.Session(input));
            var same = stored is not null && stored.Agent == adapter.Agent
                       && (session is null || stored.Session is null || stored.Session == session);
            var previous = same ? stored! : new AgentRecord { Agent = adapter.Agent };

            var result = adapter.Read(input, previous, files);
            (state, kind) = (result.State, result.Kind);

            var record = result.Record with
            {
                V = 1, Agent = adapter.Agent, Seq = previous.Seq, At = previous.At,
                // Only an id's characters: an agent's free text never reaches the label (design 22d).
                Session = Id(result.Record.Session), Model = Id(result.Record.Model),
                Began = previous.Began ?? input.Now,
                // Once per session: the folder it began in (D24), as an id.
                Project = previous.Project ?? files.Project(),
                // Its working tree too (design 26), once, as the project is.
                Tree = previous.Tree ?? (previous.Project is null ? files.Tree() : null),
            };
            record = Began(record, adapter.StartedBy(input), firstInTerminal: stored is null);
            if (adapter.StartsTurn(input) && record.TurnStart is null)
                record = record with { TurnStart = input.Now };
            // The first context seen before the first turn ends, of a session seen from its start: what a
            // request sends before any work (design 22d), rather than the first turn's end, which holds its work.
            if (record is { FromStart: true, Turns: 0, BaseCtx: null, Ctx.Used: > 0 and var first })
                record = record with { BaseCtx = first };
            // Each agent's turn ends counted here, the same for all (D21: which turn was a session's first).
            if (endsTurn)
            {
                turnMs = record.TurnStart is { } began && input.Now >= began ? input.Now - began : null;
                record = record with { Turns = previous.Turns + 1, TurnStart = null };
                ended = record;
            }
            if (stored is not null && Same(record, stored)) return null;
            // The sequence goes on across sessions in the terminal: it orders the label's values for a viewer.
            return record with { Seq = (stored?.Seq ?? 0) + 1, At = input.Now };
        });

        store.Publish(key, record =>
            labels.Set(terminal, AgentRecord.Label, record.ToLabel()));

        if (state is not null) status.Write(state, kind, adapter.Agent);

        // After the label: the viewer's state first, the history (a connection of its own) after.
        if (history is not null && ended is { Session.Length: > 0 })
            history.Record(ended, input.Now, turnMs);
    }

    /// <summary>
    /// How the session began, once, before its first turn ends: started fresh by Peguwire from another
    /// (<see cref="Origins.FromVariable"/>, for the first session in the terminal Peguwire started: a later
    /// one there inherits the variable but was not started by it), else the agent's own word for its start.
    /// Seen from its very start, its first request is a fresh one (<see cref="AgentRecord.FromStart"/>).
    /// </summary>
    AgentRecord Began(AgentRecord record, string? startedBy, bool firstInTerminal)
    {
        if (record.Origin is not null || record.Turns > 0)
            return record;
        if (firstInTerminal && From(files.Env(Origins.FromVariable)) is { } from)
            record = record with { Origin = Origins.Handoff, From = from };
        else if (startedBy is not null)
            record = record with { Origin = startedBy };
        else
            return record;
        return Origins.Fresh(record.Origin) ? record with { FromStart = true } : record;
    }

    /// <summary>A <see cref="SessionRef"/> to an agent this build knows, else null.</summary>
    internal static string? From(string? value) =>
        SessionRef.Parse(value) is { } from && Adapters.ContainsKey(from.Agent) ? value : null;

    /// <summary>A session id or model name as an id: its own characters only, else null (never an agent's prose).</summary>
    internal static string? Id(string? value) => value is not null && IdShape().IsMatch(value) ? value : null;

    [GeneratedRegex(@"^[A-Za-z0-9._:/@+\[\]-]{1,128}$")]
    private static partial Regex IdShape();

    /// <summary>Equal in everything a viewer shows (the sequence and time aside).</summary>
    internal static bool Same(AgentRecord a, AgentRecord b) =>
        JsonSerializer.Serialize(a with { Seq = 0, At = 0 }, AgentJson.Default.AgentRecord)
        == JsonSerializer.Serialize(b with { Seq = 0, At = 0 }, AgentJson.Default.AgentRecord);
}
