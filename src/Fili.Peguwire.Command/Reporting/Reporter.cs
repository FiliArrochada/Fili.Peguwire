using System.Text.Json;

namespace Fili.Peguwire.Command.Reporting;

/// <summary>Keeps each terminal's last record, so a call that changes nothing sets nothing.</summary>
internal interface IRecordStore
{
    /// <summary>Runs <paramref name="update"/> on the stored record (null when none) under a lock; a non-null result is stored.</summary>
    void Update(string key, Func<AgentRecord?, AgentRecord?> update);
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
internal sealed class Reporter(IAgentFiles files, IRecordStore store, ILabelSink labels, IStatusOut status, IHistorySink? history = null)
{
    public static readonly IReadOnlyDictionary<string, IAgentAdapter> Adapters =
        new IAgentAdapter[] { new ClaudeAdapter(), new CodexAdapter(), new GeminiAdapter(), new OpenCodeAdapter(), new CopilotAdapter() }
            .ToDictionary(a => a.Agent);

    public void Report(IAgentAdapter adapter, ReportInput input)
    {
        var terminal = files.Env("HC_TERMINAL_ID");
        if (string.IsNullOrEmpty(terminal)) return;

        string? state = null, kind = null;
        AgentRecord? latest = null;
        var key = $"{files.Env("HC_SESSION") ?? "default"}-{terminal}";
        store.Update(key, stored =>
        {
            var session = adapter.Session(input);
            var previous = stored is not null && stored.Agent == adapter.Agent
                           && (session is null || stored.Session is null || stored.Session == session)
                ? stored
                : new AgentRecord { Agent = adapter.Agent };

            var result = adapter.Read(input, previous, files);
            (state, kind) = (result.State, result.Kind);

            var record = result.Record with { V = 1, Agent = adapter.Agent, Seq = previous.Seq, At = previous.At };
            // Each agent's turn ends counted here, the same for all (D21: which turn was a session's first).
            if (adapter.TurnEnds.Contains(input.Event))
                record = record with { Turns = previous.Turns + 1 };
            latest = record;
            if (stored is not null && Same(record, stored)) return null;

            record = record with { Seq = previous.Seq + 1, At = input.Now };
            var json = JsonSerializer.Serialize(record, RecordJson.Default.AgentRecord);
            return labels.Set(terminal, AgentRecord.Label, Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json)))
                ? record
                : null;
        });

        if (state is not null) status.Write(state, kind, adapter.Agent);

        // After the label: the viewer's state first, the history (a connection of its own) after.
        if (history is not null && latest is { Session.Length: > 0 } ended && adapter.TurnEnds.Contains(input.Event))
            history.Record(ended, input.Now);
    }

    /// <summary>Equal in everything a viewer shows (the sequence and time aside).</summary>
    internal static bool Same(AgentRecord a, AgentRecord b) =>
        JsonSerializer.Serialize(a with { Seq = 0, At = 0 }, RecordJson.Default.AgentRecord)
        == JsonSerializer.Serialize(b with { Seq = 0, At = 0 }, RecordJson.Default.AgentRecord);
}
