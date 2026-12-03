using System.Text;
using System.Text.Json;
using Fili.Peguwire.Command.Reporting;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>Files and environment from a dictionary: a file's lines by path, variables by name.</summary>
sealed class FakeFiles : IAgentFiles
{
    public Dictionary<string, string[]> Files { get; } = new();
    public Dictionary<string, string> Vars { get; } = new() { ["HC_TERMINAL_ID"] = "t7", ["HC_SESSION"] = "scratch" };
    public List<string> Read { get; } = new();

    public string Home => "/home/dev";

    /// <summary>The project id this call runs in; none unless a test sets one.</summary>
    public string? ProjectId { get; set; }

    public string? Project() => ProjectId;

    /// <summary>The working tree's id this call runs in; none unless a test sets one.</summary>
    public string? TreeId { get; set; }

    public string? Tree() => TreeId;

    public string? Env(string name) => Vars.GetValueOrDefault(name);

    public string? LastLine(string path, string marker)
    {
        path = path.Replace('\\', '/');
        Read.Add(path);
        return Files.TryGetValue(path, out var lines) ? lines.LastOrDefault(l => l.Contains(marker)) : null;
    }
}

sealed class FakeStore : IRecordStore
{
    public Dictionary<string, AgentRecord> Records { get; } = new();
    public Dictionary<string, long> Labelled { get; } = new();

    public void Update(string key, Func<AgentRecord?, AgentRecord?> update)
    {
        if (update(Records.GetValueOrDefault(key)) is { } next) Records[key] = next;
    }

    public void Publish(string key, Func<AgentRecord, bool> label)
    {
        if (Records.GetValueOrDefault(key) is { } record && record.Seq > Labelled.GetValueOrDefault(key) && label(record))
            Labelled[key] = record.Seq;
    }
}

sealed class FakeLabels : ILabelSink
{
    public List<(string Terminal, string Key, string Value)> Set { get; } = new();
    public bool Succeeds { get; set; } = true;

    bool ILabelSink.Set(string terminal, string key, string value)
    {
        Set.Add((terminal, key, value));
        return Succeeds;
    }

    /// <summary>The last label's JSON, decoded.</summary>
    public string LastJson => Encoding.UTF8.GetString(Convert.FromBase64String(Set[^1].Value));
}

sealed class FakeStatus : IStatusOut
{
    public List<string> Written { get; } = new();

    public void Write(string state, string? kind, string app) => Written.Add($"{state}/{kind}/{app}");
}

static class Call
{
    public static ReportInput Of(string @event, string json, long now = 1_000_000) =>
        new(@event, JsonDocument.Parse(json).RootElement.Clone(), now);

    public static AgentRecord Read(IAgentAdapter adapter, string @event, string json, AgentRecord? previous = null, FakeFiles? files = null) =>
        adapter.Read(Of(@event, json), previous ?? new AgentRecord { Agent = adapter.Agent }, files ?? new FakeFiles()).Record;
}
